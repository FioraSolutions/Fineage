using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central lookup for Interlude static-mesh physics layers (#2815).
/// <see cref="StaticMeshClickOnlyName"/> blocks zero-extent (mouse) traces only;
/// <see cref="StaticMeshMoveOnlyName"/> blocks non-zero-extent (body / move) traces only.
/// </summary>
public static class L2InterludePhysicsLayers
{
    public const string StaticMeshSolidName = "StaticMesh";
    public const string StaticMeshMoveOnlyName = "StaticMeshMoveOnly";
    public const string StaticMeshClickOnlyName = "StaticMeshClickOnly";
    public const string StaticMeshBuildingsName = "StaticMeshBuildings";

    static readonly HashSet<string> _missingLogged = new HashSet<string>();

    public static bool TryGetLayerIndex(string layerName, out int layer)
    {
        layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0)
            return true;

        if (_missingLogged.Add(layerName))
        {
            Debug.LogError(
                "[L2InterludePhysicsLayers] Missing Physics layer '" + layerName
                + "'. Define it in ProjectSettings/TagManager (slots 25–26 for mixed-flag SMAs).");
        }

        return false;
    }

    public static int Bit(string layerName)
    {
        return TryGetLayerIndex(layerName, out int layer) ? 1 << layer : 0;
    }

    /// <summary>Layers that block CharacterController movement (matches <see cref="StaticMeshSolidName"/> + move-only).</summary>
    public static LayerMask TryGetBodyBlockingStaticMask()
    {
        LayerMask mask = 0;
        AddLayer(ref mask, StaticMeshSolidName);
        AddLayer(ref mask, StaticMeshMoveOnlyName);
        AddLayer(ref mask, StaticMeshBuildingsName);
        return mask;
    }

    /// <summary>Walk / spawn / grounding rays (exclude click-only shells).</summary>
    public static LayerMask TryGetGroundContactMask()
    {
        LayerMask mask = 0;
        AddLayer(ref mask, "Terrain");
        AddLayer(ref mask, StaticMeshSolidName);
        AddLayer(ref mask, StaticMeshMoveOnlyName);
        AddLayer(ref mask, "Brush");
        AddLayer(ref mask, "Default");
        AddLayer(ref mask, "AllowWalk");
        AddLayer(ref mask, "Obstacle");
        AddLayer(ref mask, "Unwalkable");
        return mask;
    }

    /// <summary>OR these bits into a camera culling mask so mixed-flag SMAs stay visible.</summary>
    public static int OrViewCullingBits(int cullingMask)
    {
        return cullingMask | Bit(StaticMeshMoveOnlyName) | Bit(StaticMeshClickOnlyName);
    }

    /// <summary>Build a mask from named layers; missing layers log once via <see cref="TryGetLayerIndex"/>.</summary>
    public static LayerMask GetMaskFromLayerNames(IReadOnlyList<string> layerNames)
    {
        LayerMask mask = 0;
        if (layerNames == null)
            return mask;
        for (int i = 0; i < layerNames.Count; i++)
            AddLayer(ref mask, layerNames[i]);
        return mask;
    }

    static void AddLayer(ref LayerMask mask, string layerName)
    {
        if (TryGetLayerIndex(layerName, out int layer))
            mask |= 1 << layer;
    }
}