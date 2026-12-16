#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Official tile water render meshes (<c>Maps/&lt;tile&gt;/&lt;tile&gt;_Water.asset</c>) are not t3d
/// StaticMeshActors. They must carry <see cref="L2WaterVolumeSurface"/> on the subtree root.
/// </summary>
public static class L2InterludeOfficialWaterSheet
{
    public static bool IsOfficialWaterSheetMesh(string tileId, Mesh mesh)
    {
        if (mesh == null || string.IsNullOrEmpty(tileId))
            return false;
        string path = AssetDatabase.GetAssetPath(mesh).Replace('\\', '/');
        string expectedSuffix = "/Maps/" + tileId + "/" + tileId + "_Water.asset";
        return path.EndsWith(expectedSuffix, System.StringComparison.OrdinalIgnoreCase);
    }

    public static void RequireMarkerOrThrow(string tileId, MeshFilter meshFilter, string staticMeshesPrefabPath)
    {
        if (meshFilter == null || meshFilter.sharedMesh == null)
            return;
        if (!IsOfficialWaterSheetMesh(tileId, meshFilter.sharedMesh))
            return;
        if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(meshFilter.gameObject))
            return;
        throw new System.InvalidOperationException(
            "[Water] tile " + tileId + ": official water mesh on GameObject '" + meshFilter.gameObject.name
            + "' in " + staticMeshesPrefabPath + " has no ancestor " + nameof(L2WaterVolumeSurface)
            + "; run L2InterludeWaterVolumes for " + tileId);
    }
}
#endif