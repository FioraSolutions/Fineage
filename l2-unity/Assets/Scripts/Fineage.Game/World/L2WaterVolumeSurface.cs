using UnityEngine;

/// <summary>
/// Marks the official Interlude WaterVolume render sheet subtree under a tile's
/// <c>StaticMeshes.prefab</c> (built by <c>L2InterludeWaterVolumes</c>). Collider sync/bake
/// must ignore any <see cref="MeshFilter"/> under this marker — water is not a t3d StaticMeshActor.
/// </summary>
public sealed class L2WaterVolumeSurface : MonoBehaviour
{
    public static bool IsInWaterVolumeSubtree(GameObject go)
    {
        if (go == null)
            return false;
        return go.GetComponentInParent<L2WaterVolumeSurface>(true) != null;
    }
}