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
        L2StaticMeshClipDistances.DrawBands bands,
        float terrainClipScale,
        L2StaticMeshLodRangeData.MeshLod meshLod)
    {
        if (flags == null)
        {
            Debug.LogError("[StaticMeshLod] null render flags on StaticMeshActor");
            return 0f;
        }

        if (flags.hasRangeForIgnoredRange && !flags.bIgnoredRange)
        {
            Debug.LogError("[StaticMeshLod] RangeForIgnoredRange without bIgnoredRange on StaticMeshActor");
        }

        if (flags.bIgnoredRange)
        {
            if (flags.hasRangeForIgnoredRange)
            {
                return L2StaticMeshLodAuthoredDistance.UuToDrawMeters(
                    flags.rangeForIgnoredRangeUu,
                    terrainClipScale,
                    "RangeForIgnoredRange");
            }

            return float.PositiveInfinity;
        }

        float bandMeters = BandLimitMeters(flags, bands);
        if (!TryMeshLodCapMeters(flags, meshLod, terrainClipScale, out float capMeters))
            return bandMeters;

        return Mathf.Min(bandMeters, capMeters);
    }

    public static float MaxDrawDistanceMeters(
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshClipDistances.DrawBands bands)
    {
        float terrainClipScale = InterludeWorldViewDistance.Current.TerrainClipScale;
        return MaxDrawDistanceMeters(flags, bands, terrainClipScale, default);
    }

    public static bool ShouldCull(
        float distanceMeters,
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshClipDistances.DrawBands bands,
        float terrainClipScale,
        L2StaticMeshLodRangeData.MeshLod meshLod)
    {
        float max = MaxDrawDistanceMeters(flags, bands, terrainClipScale, meshLod);
        if (float.IsPositiveInfinity(max))
            return false;
        return distanceMeters > max;
    }

    public static bool ShouldCull(
        float distanceMeters,
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshClipDistances.DrawBands bands)
    {
        return ShouldCull(distanceMeters, flags, bands, InterludeWorldViewDistance.Current.TerrainClipScale, default);
    }

    static float BandLimitMeters(L2InterludeStaticMeshActorRender flags, L2StaticMeshClipDistances.DrawBands bands)
    {
        if (flags.hasL2LodViewDuration && flags.hasL2CurrentLod && flags.l2CurrentLod > 0)
            return bands.StaticMeshMeters;

        if (flags.hasL2LodViewDuration)
            return bands.StaticMeshLodMeters;

        return bands.StaticMeshMeters;
    }

    /// <summary>
    /// Retail per-mesh LodRange cap for actors under the official L2 LOD path (LodRange01 for lod &lt;= 0, LodRange02 for lod 1).
    /// </summary>
    static bool TryMeshLodCapMeters(
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshLodRangeData.MeshLod meshLod,
        float terrainClipScale,
        out float capMeters)
    {
        capMeters = 0f;
        if (!flags.hasL2LodViewDuration || meshLod.IsEmpty)
            return false;

        int lod = flags.hasL2CurrentLod ? flags.l2CurrentLod : -1;
        float authoredUu;
        string label;
        if (lod <= 0)
        {
            if (!meshLod.HasLodRange01)
                return false;
            authoredUu = meshLod.LodRange01Uu;
            label = "LodRange01";
        }
        else if (lod == 1)
        {
            if (!meshLod.HasLodRange02)
                return false;
            authoredUu = meshLod.LodRange02Uu;
            label = "LodRange02";
        }
        else
        {
            return false;
        }

        capMeters = L2StaticMeshLodAuthoredDistance.UuToDrawMeters(authoredUu, terrainClipScale, label);
        if (float.IsPositiveInfinity(capMeters))
            return false;

        return true;
    }
}