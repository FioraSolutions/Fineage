using UnityEngine;

/// <summary>
/// UE2 StaticMeshActor display / Lineage LOD flags baked from the tile t3d (#1688).
/// Runtime tile bind also refreshes from <see cref="L2StaticMeshRenderFlagsData"/>.
/// </summary>
public sealed class L2InterludeStaticMeshActorRender : MonoBehaviour
{
    public bool bUnlit;
    public bool bShadowCast = true;
    public bool bStaticLighting = true;
    public bool bIgnoredRange;
    public bool hasL2LodViewDuration;
    public float l2LodViewDuration;
    public bool hasL2CurrentLod;
    public int l2CurrentLod;
    public bool hasRangeForIgnoredRange;
    public float rangeForIgnoredRangeUu;
    public bool hasStaticMeshInstance;

    public void CopyFrom(L2StaticMeshActorRenderDefaults source)
    {
        bUnlit = source.bUnlit;
        bShadowCast = source.bShadowCast;
        bStaticLighting = source.bStaticLighting;
        bIgnoredRange = source.bIgnoredRange;
        hasL2LodViewDuration = source.hasL2LodViewDuration;
        l2LodViewDuration = source.l2LodViewDuration;
        hasL2CurrentLod = source.hasL2CurrentLod;
        l2CurrentLod = source.l2CurrentLod;
        hasRangeForIgnoredRange = source.hasRangeForIgnoredRange;
        rangeForIgnoredRangeUu = source.rangeForIgnoredRangeUu;
        hasStaticMeshInstance = source.hasStaticMeshInstance;
    }
}