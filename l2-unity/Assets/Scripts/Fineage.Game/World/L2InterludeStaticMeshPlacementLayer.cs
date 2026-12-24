using System;
using UnityEngine;

/// <summary>
/// Unity layer for baked StaticMeshActor placements. Matches committed Interlude tiles:
/// <c>bBlockZeroExtentTraces</c> → StaticMesh (walk / pick), otherwise Ignore Raycast.
/// Applied at placement bake time and reaffirmed in the collider pass for every actor.
/// </summary>
public static class L2InterludeStaticMeshPlacementLayer
{
    public const string StaticMeshLayerName = "StaticMesh";
    public const string IgnoreRaycastLayerName = "Ignore Raycast";

    public static int ResolveLayerIndex(L2InterludeStaticMeshActorCollision flags)
    {
        bool blockZeroExtent = flags == null || flags.bBlockZeroExtentTraces;
        string layerName = blockZeroExtent ? StaticMeshLayerName : IgnoreRaycastLayerName;
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
        {
            throw new InvalidOperationException(
                "[StaticMesh] Unity layer '" + layerName + "' is missing (Project Settings > Tags and Layers)");
        }

        return layer;
    }

    public static void Apply(GameObject placementRoot, L2InterludeStaticMeshActorCollision flags)
    {
        if (placementRoot == null)
            throw new ArgumentNullException(nameof(placementRoot));
        placementRoot.layer = ResolveLayerIndex(flags);
    }
}