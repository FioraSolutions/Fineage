using UnityEngine;

/// <summary>
/// Solid world geometry that may hide <see cref="EntityClick"/> / drops along the mouse ray (#3054).
/// Intentionally narrower than <see cref="L2NameplateOcclusionMask"/> (no bodies)
/// and different from move <c>~clickThroughMask</c> (excludes <c>EntityClick</c>; move also click-throughs <c>Obstacle</c>).
/// </summary>
public static class WorldPointerBlockerMask
{
    /// <summary>
    /// Visible solids (terrain, buildings, baked walk/unwalk shells). Excludes <c>Obstacle</c>:
    /// no committed map geometry uses physics layer Obstacle (<c>m_Layer: 9</c>); scene
    /// <c>clickThroughMask</c> treats Obstacle as click-through for move, and the layer is
    /// reserved for legacy/invisible volumes — must not block picking mobs behind them.
    /// </summary>
    public static readonly string[] BlockerLayerNames =
    {
        "Default",
        "Terrain",
        "StaticMesh",
        "StaticMeshBuildings",
        "Brush",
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
        "Obstacle",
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