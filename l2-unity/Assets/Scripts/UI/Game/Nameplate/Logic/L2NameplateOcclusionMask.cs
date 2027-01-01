using UnityEngine;

/// <summary>
/// Layer mask for camera→head nameplate occlusion (world geometry + character bodies).
/// <c>EntityClick</c> triggers are pick volumes only — not solid occluders (#3048).
/// </summary>
public static class L2NameplateOcclusionMask
{
    public static readonly string[] RequiredLayerNames =
    {
        "Terrain",
        L2InterludePhysicsLayers.StaticMeshSolidName,
        L2InterludePhysicsLayers.StaticMeshClickOnlyName,
        L2InterludePhysicsLayers.StaticMeshBuildingsName,
        "Brush",
        "Obstacle",
        "Entity",
        "Player",
    };

    public static bool TryGetMask(out LayerMask mask)
    {
        mask = 0;
        for (int i = 0; i < RequiredLayerNames.Length; i++)
        {
            string layerName = RequiredLayerNames[i];
            if (!L2InterludePhysicsLayers.TryGetLayerIndex(layerName, out int layer))
                return false;

            mask |= 1 << layer;
        }

        return true;
    }
}