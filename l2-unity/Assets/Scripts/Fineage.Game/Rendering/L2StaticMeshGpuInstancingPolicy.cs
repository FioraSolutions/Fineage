using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// When a baked StaticMeshActor can share GPU instancing without breaking per-actor materials (#1692).
/// </summary>
public static class L2StaticMeshGpuInstancingPolicy
{
    public static bool CanShareGpuInstancing(
        MeshRenderer renderer,
        L2InterludeStaticMeshActorRender flags)
    {
        if (renderer == null || flags == null)
            return false;

        if (flags.bUnlit)
            return false;

        if (renderer.GetComponent<L2StaticMeshSway>() != null)
            return false;

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
            return false;

        Material[] mats = renderer.sharedMaterials;
        if (mats == null || mats.Length != 1 || mats[0] == null)
            return false;

        return SupportsInstancing(mats[0]);
    }

    public static void AuditAndEnableMaterialInstancing(MeshRenderer renderer, L2InterludeStaticMeshActorRender flags)
    {
        if (!CanShareGpuInstancing(renderer, flags))
            return;

        Material mat = renderer.sharedMaterial;
        if (mat == null || mat.enableInstancing)
            return;

        if (!SupportsInstancing(mat))
        {
            Debug.LogError("[StaticMeshInstancing] material does not support GPU instancing: " + mat.name
                + " on " + renderer.gameObject.name);
            return;
        }

        mat.enableInstancing = true;
    }

    static bool SupportsInstancing(Material material)
    {
        if (material.shader == null)
            return false;
        return material.shader.name.StartsWith("L2/World/", System.StringComparison.Ordinal)
            || material.shader.name.StartsWith("Universal Render Pipeline/", System.StringComparison.Ordinal);
    }
}