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
        "Brush",
        L2InterludePhysicsLayers.StaticMeshSolidName,
        L2InterludePhysicsLayers.StaticMeshClickOnlyName,
        L2InterludePhysicsLayers.StaticMeshBuildingsName,
        "AllowWalk",
        "Unwalkable",
    };

    /// <summary>Layers in <see cref="L2NameplateOcclusionMask"/> that are solid world blockers.</summary>
    public static readonly string[] NameplateSolidLayerNames =
    {
        "Terrain",
        L2InterludePhysicsLayers.StaticMeshSolidName,
        L2InterludePhysicsLayers.StaticMeshClickOnlyName,
        L2InterludePhysicsLayers.StaticMeshBuildingsName,
        "Brush",
        "Obstacle",
    };

    /// <summary>
    /// Ground-click and move rays use <c>World</c> <c>_clickThroughMask</c> (see <see cref="EntityPick.TryPickMove"/>):
    /// zero-extent mouse paths pass through <c>StaticMeshMoveOnly</c> but are blocked by
    /// <c>StaticMesh</c> / <c>StaticMeshClickOnly</c>. That mask is separate from this blocker list.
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

    public static bool TryGetMask(out LayerMask mask)
    {
        mask = 0;
        for (int i = 0; i < BlockerLayerNames.Length; i++)
        {
            if (!L2InterludePhysicsLayers.TryGetLayerIndex(BlockerLayerNames[i], out int layer))
                return false;

            mask |= 1 << layer;
        }

        return true;
    }
}