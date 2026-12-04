#if (UNITY_EDITOR)
using UnityEngine;

/// <summary>
/// Every baked tile terrain must be on the <c>Terrain</c> physics layer. The nameplate occlusion ray, the ground
/// query helpers and the lobby material guard all find the ground by layer name, so a tile that lands on
/// <c>Default</c> is invisible to them even though its collider is there (regression <c>4f279f9010</c>, #1987).
/// </summary>
public static class L2TerrainLayerContract
{
    public const string LayerName = "Terrain";

    /// <summary>Layer index, or a thrown error naming the missing project layer. Never returns a stand-in.</summary>
    public static int RequireLayer(string what)
    {
        int layer = LayerMask.NameToLayer(LayerName);
        if (layer >= 0)
            return layer;
        throw new System.InvalidOperationException(
            "[Interlude terrain] " + what + ": Physics layer '" + LayerName
            + "' is missing from ProjectSettings/TagManager.asset, so the terrain cannot join the ground layer contract.");
    }

    /// <summary>Puts the baked terrain root on the ground layer. Returns the layer index it used.</summary>
    public static int Apply(GameObject terrainRoot, string tileId)
    {
        if (terrainRoot == null)
            throw new System.ArgumentNullException(nameof(terrainRoot), "[Interlude terrain] " + tileId + ": no terrain root to layer.");

        int layer = RequireLayer(tileId);
        terrainRoot.layer = layer;
        return layer;
    }
}
#endif
