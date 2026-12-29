using UnityEngine;

/// <summary>
/// Solid world geometry that may hide <see cref="EntityClick"/> / drops along the mouse ray (#3054).
/// Intentionally narrower than <see cref="L2NameplateOcclusionMask"/> (no bodies)
/// and different from move <c>~clickThroughMask</c> (includes <c>Obstacle</c> / buildings, excludes <c>EntityClick</c>).
/// </summary>
public static class WorldPointerBlockerMask
{
    public static readonly string[] BlockerLayerNames =
    {
        "Default",
        "Terrain",
        "StaticMesh",
        "StaticMeshBuildings",
        "Brush",
        "Obstacle",
        "AllowWalk",
        "Unwalkable",
    };

    /// <summary>Layers in <see cref="L2NameplateOcclusionMask"/> that are solid world blockers.</summary>
    public static readonly string[] NameplateSolidLayerNames =
    {
        "Terrain",
        "StaticMesh",
        "StaticMeshBuildings",
        "Brush",
        "Obstacle",
    };

    /// <summary>
    /// Move ray <c>~clickThroughMask</c> from <c>World</c> scene defaults: walkable sheets but
    /// click-through <c>Obstacle</c>, <c>Entity</c>, and bodies — unsuitable as the pick blocker mask.
    /// </summary>
    public static readonly string[] ExcludedFromBlockersComparedToMoveMask =
    {
        "Entity",
        "Player",
        "EntityClick",
        "DropItem",
        "Deco",
        "Water",
        "UI",
        "TransparentFX",
        "Ignore Raycast",
    };

    static bool _missingLayerLogged;

    public static bool TryGetMask(out LayerMask mask)
    {
        mask = 0;
        for (int i = 0; i < BlockerLayerNames.Length; i++)
        {
            int layer = LayerMask.NameToLayer(BlockerLayerNames[i]);
            if (layer < 0)
            {
                if (!_missingLayerLogged)
                {
                    _missingLayerLogged = true;
                    FineageLog.Error(
                        FineageLogCategory.World,
                        "WorldPointerBlockerMask: missing Physics layer '"
                        + BlockerLayerNames[i]
                        + "'. Pointer pick blockers are disabled until ProjectSettings/TagManager defines it.");
                }

                return false;
            }

            mask |= 1 << layer;
        }

        return true;
    }
}